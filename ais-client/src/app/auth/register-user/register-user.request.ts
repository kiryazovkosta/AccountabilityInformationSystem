export interface RegisterUserRequest {
    username: string;
    email: string;
    firstName: string
    middleName?: string;
    lastName: string;
    password: string;
    confirmPassword: string;
    enable2Fa: boolean;
}

export interface RegisterUserFormRequest {
    username: string;
    email: string;
    firstName: string
    middleName: string;
    lastName: string;
    password: string;
    confirmPassword: string;
    enable2Fa: boolean;
}

export function toRegisterUserFormRequest(request: RegisterUserRequest) {
    return {
        ...request,
        middleName: request.middleName ?? ''
    };
}

export function toRegisterUserRequest(required: RegisterUserFormRequest) {
    return {
        ...required,
        middleName: required.middleName || undefined
    };
}